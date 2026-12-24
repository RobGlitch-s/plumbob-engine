#include <SDL3/SDL.h>
#include <SDL3/SDL_main.h>
#include <stdlib.h>

#define WIDTH 64
#define HEIGHT 48
#define TEXTURES 8
#define SLOTS 3
#define MARKER 200

static void *check(void *value, const char *step)
{
    if (!value) {
        SDL_Log("%s failed: %s", step, SDL_GetError());
        SDL_Quit();
        exit(2);
    }
    return value;
}

static SDL_GPUShader *shader(SDL_GPUDevice *device, const char *path, SDL_GPUShaderStage stage, Uint32 samplers, Uint32 buffers)
{
    size_t size;
    void *code = check(SDL_LoadFile(path, &size), path);
    SDL_GPUShaderCreateInfo info = {
        .code = code, .code_size = size, .entrypoint = "main", .format = SDL_GPU_SHADERFORMAT_DXIL,
        .stage = stage, .num_samplers = samplers, .num_storage_buffers = buffers
    };
    SDL_GPUShader *result = check(SDL_CreateGPUShader(device, &info), path);
    SDL_free(code);
    return result;
}

static int texture_index(int draw, int slot)
{
    static const int offset[SLOTS] = { 0, 1, 3 };
    return (draw + offset[slot]) % TEXTURES;
}

static int repeats(int draw, int slot)
{
    return (draw >> slot) & 1;
}

static Uint8 texel(int texture, int column)
{
    return (Uint8)((texture * 2 + column + 1) * 8);
}

int main(int argc, char **argv)
{
    if (argc < 3) {
        SDL_Log("usage: DescriptorHeapTest vertex.dxil fragment.dxil [--debug]");
        return 2;
    }
    check(SDL_Init(SDL_INIT_VIDEO) ? argv : NULL, "SDL_Init");
    SDL_GPUDevice *device = check(SDL_CreateGPUDevice(SDL_GPU_SHADERFORMAT_DXIL, argc > 3, "direct3d12"), "SDL_CreateGPUDevice");
    SDL_Log("%s on %s", SDL_GetRevision(),
        SDL_GetStringProperty(SDL_GetGPUDeviceProperties(device), SDL_PROP_GPU_DEVICE_NAME_STRING, "unknown device"));

    SDL_GPUColorTargetDescription target = { .format = SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM };
    SDL_GPUGraphicsPipelineCreateInfo pipeline_info = {
        .vertex_shader = shader(device, argv[1], SDL_GPU_SHADERSTAGE_VERTEX, 0, 1),
        .fragment_shader = shader(device, argv[2], SDL_GPU_SHADERSTAGE_FRAGMENT, SLOTS, 0),
        .primitive_type = SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
        .target_info = { .color_target_descriptions = &target, .num_color_targets = 1 }
    };
    SDL_GPUGraphicsPipeline *pipeline = check(SDL_CreateGPUGraphicsPipeline(device, &pipeline_info), "SDL_CreateGPUGraphicsPipeline");

    SDL_GPUSampler *samplers[2];
    for (int i = 0; i < 2; i++) {
        SDL_GPUSamplerAddressMode mode = i ? SDL_GPU_SAMPLERADDRESSMODE_REPEAT : SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE;
        SDL_GPUSamplerCreateInfo info = { .address_mode_u = mode, .address_mode_v = mode, .address_mode_w = mode };
        samplers[i] = check(SDL_CreateGPUSampler(device, &info), "SDL_CreateGPUSampler");
    }

    SDL_GPUBufferCreateInfo marker_info = { .usage = SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ, .size = 16 };
    SDL_GPUBuffer *marker = check(SDL_CreateGPUBuffer(device, &marker_info), "SDL_CreateGPUBuffer");
    SDL_GPUTransferBufferCreateInfo upload_info = { .usage = SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, .size = (TEXTURES + 1) * 512 };
    SDL_GPUTransferBuffer *upload = check(SDL_CreateGPUTransferBuffer(device, &upload_info), "SDL_CreateGPUTransferBuffer");
    Uint8 *bytes = check(SDL_MapGPUTransferBuffer(device, upload, false), "SDL_MapGPUTransferBuffer");
    SDL_memset(bytes, 0, upload_info.size);
    *(float *)bytes = MARKER / 255.0f;
    for (int i = 0; i < TEXTURES; i++) {
        SDL_memset(bytes + (i + 1) * 512, texel(i, 0), 4);
        SDL_memset(bytes + (i + 1) * 512 + 4, texel(i, 1), 4);
    }
    SDL_UnmapGPUTransferBuffer(device, upload);

    SDL_GPUCommandBuffer *commands = check(SDL_AcquireGPUCommandBuffer(device), "SDL_AcquireGPUCommandBuffer");
    SDL_GPUCopyPass *copy = SDL_BeginGPUCopyPass(commands);
    SDL_UploadToGPUBuffer(copy,
        &(SDL_GPUTransferBufferLocation){ .transfer_buffer = upload },
        &(SDL_GPUBufferRegion){ .buffer = marker, .size = 16 }, false);
    SDL_GPUTexture *textures[TEXTURES];
    for (int i = 0; i < TEXTURES; i++) {
        SDL_GPUTextureCreateInfo info = {
            .format = SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM, .usage = SDL_GPU_TEXTUREUSAGE_SAMPLER,
            .width = 2, .height = 1, .layer_count_or_depth = 1, .num_levels = 1
        };
        textures[i] = check(SDL_CreateGPUTexture(device, &info), "SDL_CreateGPUTexture");
        SDL_UploadToGPUTexture(copy,
            &(SDL_GPUTextureTransferInfo){ .transfer_buffer = upload, .offset = (Uint32)(i + 1) * 512 },
            &(SDL_GPUTextureRegion){ .texture = textures[i], .w = 2, .h = 1, .d = 1 }, false);
    }
    SDL_EndGPUCopyPass(copy);

    SDL_GPUTextureCreateInfo canvas_info = {
        .format = SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM, .usage = SDL_GPU_TEXTUREUSAGE_COLOR_TARGET,
        .width = WIDTH, .height = HEIGHT, .layer_count_or_depth = 1, .num_levels = 1
    };
    SDL_GPUTexture *canvas = check(SDL_CreateGPUTexture(device, &canvas_info), "SDL_CreateGPUTexture");
    SDL_GPUColorTargetInfo canvas_target = { .texture = canvas, .load_op = SDL_GPU_LOADOP_CLEAR, .store_op = SDL_GPU_STOREOP_STORE };
    SDL_GPURenderPass *pass = SDL_BeginGPURenderPass(commands, &canvas_target, 1, NULL);
    SDL_BindGPUGraphicsPipeline(pass, pipeline);
    SDL_BindGPUVertexStorageBuffers(pass, 0, &marker, 1);
    for (int draw = 0; draw < WIDTH * HEIGHT; draw++) {
        SDL_GPUTextureSamplerBinding bindings[SLOTS];
        for (int slot = 0; slot < SLOTS; slot++) {
            bindings[slot].texture = textures[texture_index(draw, slot)];
            bindings[slot].sampler = samplers[repeats(draw, slot)];
        }
        SDL_BindGPUFragmentSamplers(pass, 0, bindings, SLOTS);
        SDL_SetGPUViewport(pass, &(SDL_GPUViewport){ (float)(draw % WIDTH), (float)(draw / WIDTH), 1, 1, 0, 1 });
        SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
    }
    SDL_EndGPURenderPass(pass);

    SDL_GPUTransferBufferCreateInfo download_info = { .usage = SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, .size = WIDTH * HEIGHT * 4 };
    SDL_GPUTransferBuffer *download = check(SDL_CreateGPUTransferBuffer(device, &download_info), "SDL_CreateGPUTransferBuffer");
    copy = SDL_BeginGPUCopyPass(commands);
    SDL_DownloadFromGPUTexture(copy,
        &(SDL_GPUTextureRegion){ .texture = canvas, .w = WIDTH, .h = HEIGHT, .d = 1 },
        &(SDL_GPUTextureTransferInfo){ .transfer_buffer = download });
    SDL_EndGPUCopyPass(copy);
    SDL_GPUFence *fence = check(SDL_SubmitGPUCommandBufferAndAcquireFence(commands), "SDL_SubmitGPUCommandBufferAndAcquireFence");
    check(SDL_WaitForGPUFences(device, true, &fence, 1) ? argv : NULL, "SDL_WaitForGPUFences");

    const Uint8 *pixels = check(SDL_MapGPUTransferBuffer(device, download, false), "SDL_MapGPUTransferBuffer");
    int wrong = 0;
    for (int draw = 0; draw < WIDTH * HEIGHT; draw++) {
        Uint8 expected[4];
        for (int slot = 0; slot < SLOTS; slot++) {
            expected[slot] = texel(texture_index(draw, slot), !repeats(draw, slot));
        }
        expected[3] = MARKER;
        const Uint8 *actual = pixels + draw * 4;
        if (SDL_memcmp(actual, expected, 4) != 0 && wrong++ < 4) {
            SDL_Log("draw %d: expected %d,%d,%d,%d but got %d,%d,%d,%d", draw,
                expected[0], expected[1], expected[2], expected[3], actual[0], actual[1], actual[2], actual[3]);
        }
    }
    SDL_Log("%d of %d draws wrong", wrong, WIDTH * HEIGHT);
    return wrong ? 1 : 0;
}
